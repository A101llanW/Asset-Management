using System;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Services;
using AssetManagement.Application.ViewModels;
using NUnit.Framework;

namespace AssetManagement.Tests.Helpers
{
    [TestFixture]
    public class ApprovalWorkflowSelfApproveTests
    {
        private const string Requester = "user-requester";
        private const string Other = "user-other";
        private const int StageRoleId = 7;
        private const int OtherRoleId = 9;

        [Test]
        public void EnsureUserCanApprove_Purchase_SelfRequesterWhoIsStageUser_IsBlocked()
        {
            // Current behaviour: self-approval is blocked unless break-glass admin bypass + Settings.AllowAdminSelfApproval.
            var ex = Assert.Throws<BusinessException>(() => ApprovalWorkflowHelper.EnsureUserCanApprove(
                StageRoleId,
                false,
                StageRoleId,
                Requester,
                Requester,
                Requester,
                ApprovalProcessCodes.Purchase));
            Assert.AreEqual("The requester cannot approve their own requisition.", ex.Message);
        }

        [Test]
        public void EnsureUserCanApprove_Transfer_SelfRequesterWhoIsStageUser_IsBlocked()
        {
            // Current behaviour: self-approval is blocked unless break-glass admin bypass + Settings.AllowAdminSelfApproval.
            var ex = Assert.Throws<BusinessException>(() => ApprovalWorkflowHelper.EnsureUserCanApprove(
                StageRoleId,
                false,
                StageRoleId,
                Requester,
                Requester,
                Requester,
                ApprovalProcessCodes.Transfer));
            Assert.AreEqual("The requester cannot approve their own transfer request.", ex.Message);
        }

        [Test]
        public void EnsureUserCanApprove_Disposal_SelfRequesterWhoIsStageUser_IsBlocked()
        {
            // Current behaviour: self-approval is blocked unless break-glass admin bypass + Settings.AllowAdminSelfApproval.
            var ex = Assert.Throws<BusinessException>(() => ApprovalWorkflowHelper.EnsureUserCanApprove(
                StageRoleId,
                false,
                StageRoleId,
                Requester,
                Requester,
                Requester,
                ApprovalProcessCodes.Disposal));
            Assert.AreEqual("The requester cannot approve their own disposal request.", ex.Message);
        }

        [Test]
        public void EnsureUserCanApprove_Transfer_SelfRequesterWithMatchingRole_IsBlocked()
        {
            var ex = Assert.Throws<BusinessException>(() => ApprovalWorkflowHelper.EnsureUserCanApprove(
                StageRoleId,
                false,
                StageRoleId,
                null,
                Requester,
                Requester,
                ApprovalProcessCodes.Transfer));
            Assert.AreEqual("The requester cannot approve their own transfer request.", ex.Message);
        }

        [Test]
        public void EnsureUserCanApprove_Transfer_SelfRequesterNotStageApprover_ThrowsSelfMessage()
        {
            // The self-approval block runs before the stage check, so the requester gets the self message.
            var ex = Assert.Throws<BusinessException>(() => ApprovalWorkflowHelper.EnsureUserCanApprove(
                StageRoleId,
                false,
                StageRoleId,
                Other,
                Requester,
                Requester,
                ApprovalProcessCodes.Transfer));
            Assert.AreEqual("The requester cannot approve their own transfer request.", ex.Message);
        }

        [Test]
        public void EnsureUserCanApprove_Disposal_SelfRequesterWrongRole_ThrowsSelfMessage()
        {
            var ex = Assert.Throws<BusinessException>(() => ApprovalWorkflowHelper.EnsureUserCanApprove(
                OtherRoleId,
                false,
                StageRoleId,
                null,
                Requester,
                Requester,
                ApprovalProcessCodes.Disposal));
            Assert.AreEqual("The requester cannot approve their own disposal request.", ex.Message);
        }

        [Test]
        public void EnsureUserCanApprove_Transfer_OtherUserAsStageApprover_Succeeds()
        {
            Assert.DoesNotThrow(() => ApprovalWorkflowHelper.EnsureUserCanApprove(
                StageRoleId,
                false,
                StageRoleId,
                Other,
                Requester,
                Other,
                ApprovalProcessCodes.Transfer));
        }
    }
}
